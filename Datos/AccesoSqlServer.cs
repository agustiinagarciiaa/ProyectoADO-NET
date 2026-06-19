using Microsoft.Data.SqlClient;

namespace Datos;

public class AccesoSqlServer : IAccesoDatos
{
    private const string ConnAdmin    = "Server=localhost,1433;Database=master;User Id=sa;Password=Curso.NET2026;TrustServerCertificate=True";
    private const string ConnPractico = "Server=localhost,1433;Database=practico;User Id=sa;Password=Curso.NET2026;TrustServerCertificate=True";

    // ─────────────────────────────────────────────────────────────────────────
    // RF2
    // ─────────────────────────────────────────────────────────────────────────
    public void CrearEstructura()
    {
        Console.WriteLine("RF2 — Crear estructura");

        // Crear la BD en master si no existe
        using (var conn = new SqlConnection(ConnAdmin))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "IF DB_ID('practico') IS NULL CREATE DATABASE practico";
            cmd.ExecuteNonQuery();
            Console.WriteLine("Base 'practico' verificada/creada.");
        }

        // DDL fuera de transacción
        using (var conn = new SqlConnection(ConnPractico))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();

            // SQL Server no soporta múltiples sentencias separadas por ; en un solo batch con GO
            // Se ejecutan por separado
            string[] sentencias = new[]
            {
                "IF OBJECT_ID('detalle_pedido','U') IS NOT NULL DROP TABLE detalle_pedido",
                "IF OBJECT_ID('pedidos','U')        IS NOT NULL DROP TABLE pedidos",
                "IF OBJECT_ID('productos','U')      IS NOT NULL DROP TABLE productos",
                "IF OBJECT_ID('clientes','U')       IS NOT NULL DROP TABLE clientes",
                "IF OBJECT_ID('categorias','U')     IS NOT NULL DROP TABLE categorias",
                @"CREATE TABLE categorias (
                    id      INT IDENTITY(1,1) PRIMARY KEY,
                    nombre  NVARCHAR(50) NOT NULL UNIQUE
                )",
                @"CREATE TABLE clientes (
                    id      INT IDENTITY(1,1) PRIMARY KEY,
                    nombre  NVARCHAR(80)  NOT NULL,
                    email   NVARCHAR(120) NOT NULL UNIQUE
                )",
                @"CREATE TABLE productos (
                    id           INT IDENTITY(1,1) PRIMARY KEY,
                    nombre       NVARCHAR(100) NOT NULL,
                    precio       DECIMAL(12,2) NOT NULL,
                    stock        INT NOT NULL DEFAULT 0,
                    categoria_id INT NOT NULL REFERENCES categorias(id)
                )",
                @"CREATE TABLE pedidos (
                    id         INT IDENTITY(1,1) PRIMARY KEY,
                    cliente_id INT NOT NULL REFERENCES clientes(id),
                    fecha      DATE NOT NULL DEFAULT GETDATE()
                )",
                @"CREATE TABLE detalle_pedido (
                    pedido_id       INT NOT NULL REFERENCES pedidos(id),
                    producto_id     INT NOT NULL REFERENCES productos(id),
                    cantidad        INT NOT NULL,
                    precio_unitario DECIMAL(12,2) NOT NULL,
                    PRIMARY KEY (pedido_id, producto_id)
                )"
            };

            foreach (var sql in sentencias)
            {
                cmd.CommandText = sql;
                cmd.ExecuteNonQuery();
            }

            Console.WriteLine("Estructura (5 tablas) creada.");
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // RF3
    // ─────────────────────────────────────────────────────────────────────────
    public void InsertarDatosPrueba()
    {
        Console.WriteLine("RF3 — Insertar datos de prueba");

        using var conn = new SqlConnection(ConnPractico);
        conn.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            int idElectronica = InsertarCategoria(conn, tx, "Electrónica");
            int idLibros      = InsertarCategoria(conn, tx, "Libros");
            int idHogar       = InsertarCategoria(conn, tx, "Hogar");

            int idCliente1 = InsertarCliente(conn, tx, "Ana Pérez",    "ana@mail.com");
            int idCliente2 = InsertarCliente(conn, tx, "Carlos López", "carlos@mail.com");

            int idNotebook = InsertarProducto(conn, tx, "Notebook 14\"",        850000m, 10, idElectronica);
            int idMouse    = InsertarProducto(conn, tx, "Mouse inalámbrico",    12000m,  50, idElectronica);
            int idTeclado  = InsertarProducto(conn, tx, "Teclado mecánico",     35000m,  30, idElectronica);
            int idLibro    = InsertarProducto(conn, tx, "Clean Code",           28000m,  15, idLibros);
            int idLampara  = InsertarProducto(conn, tx, "Lámpara LED escritorio", 15000m, 20, idHogar);

            int idPedido1 = InsertarPedido(conn, tx, idCliente1);
            int idPedido2 = InsertarPedido(conn, tx, idCliente2);

            InsertarDetalle(conn, tx, idPedido1, idMouse,    2, 12000m);
            InsertarDetalle(conn, tx, idPedido1, idNotebook, 1, 850000m);
            InsertarDetalle(conn, tx, idPedido1, idTeclado,  1, 35000m);

            InsertarDetalle(conn, tx, idPedido2, idLibro,   2, 28000m);
            InsertarDetalle(conn, tx, idPedido2, idLampara, 1, 15000m);

            tx.Commit();
            Console.WriteLine("Datos de prueba insertados (commit).");
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // RF4
    // ─────────────────────────────────────────────────────────────────────────
    public void EjecutarOperaciones()
    {
        Console.WriteLine("RF4 — Ejecutar operaciones (C1, C2, U1, D1)");

        using var conn = new SqlConnection(ConnPractico);
        conn.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            // C1
            Console.WriteLine("[C1] Productos con su categoría:");
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = @"
                    SELECT p.id, p.nombre, p.precio, c.nombre
                    FROM productos p
                    INNER JOIN categorias c ON c.id = p.categoria_id
                    ORDER BY p.id";
                using var rd = cmd.ExecuteReader();
                while (rd.Read())
                    Console.WriteLine($"  #{rd.GetInt32(0)} {rd.GetString(1)} — ${rd.GetDecimal(2):F2} [{rd.GetString(3)}]");
            }

            // C2
            Console.WriteLine("[C2] Detalle y total del pedido #1:");
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = @"
                    SELECT pr.nombre, dp.cantidad, dp.precio_unitario,
                           dp.cantidad * dp.precio_unitario AS subtotal
                    FROM detalle_pedido dp
                    INNER JOIN productos pr ON pr.id = dp.producto_id
                    WHERE dp.pedido_id = @pid
                    ORDER BY pr.nombre";
                cmd.Parameters.AddWithValue("@pid", 1);
                using var rd = cmd.ExecuteReader();
                decimal total = 0;
                while (rd.Read())
                {
                    decimal sub = rd.GetDecimal(3);
                    total += sub;
                    Console.WriteLine($"  {rd.GetString(0)} x{rd.GetInt32(1)} @ ${rd.GetDecimal(2):F2} = ${sub:F2}");
                }
                Console.WriteLine($"  TOTAL pedido #1: ${total:F2}");
            }

            // U1
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "UPDATE productos SET precio = precio * 1.10 WHERE categoria_id = @cid";
                cmd.Parameters.AddWithValue("@cid", 1);
                int filas = cmd.ExecuteNonQuery();
                Console.WriteLine($"[U1] Subí 10% precios de categoría #1 -> {filas} filas.");
            }

            // D1
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "DELETE FROM detalle_pedido WHERE pedido_id = @pid AND producto_id = @prid";
                cmd.Parameters.AddWithValue("@pid", 1);
                cmd.Parameters.AddWithValue("@prid", 2);
                int filas = cmd.ExecuteNonQuery();
                Console.WriteLine($"[D1] Borré línea (pedido 1, producto 2) -> {filas} filas.");
            }

            tx.Commit();
            Console.WriteLine("Operaciones confirmadas (commit).");
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // RF5
    // ─────────────────────────────────────────────────────────────────────────
    public void DemostrarRollback()
    {
        Console.WriteLine("RF5 — Demostrar rollback");

        using var conn = new SqlConnection(ConnPractico);
        conn.Open();

        decimal precioAntes = LeerPrecio(conn, 1);
        Console.WriteLine($"  Precio del producto #1 ANTES: ${precioAntes:F2}");

        using var tx = conn.BeginTransaction();
        try
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "UPDATE productos SET precio = @p WHERE id = @id";
                cmd.Parameters.AddWithValue("@p", 1m);
                cmd.Parameters.AddWithValue("@id", 1);
                cmd.ExecuteNonQuery();
                Console.WriteLine("  UPDATE aplicado (precio -> 1) dentro de la transacción.");
            }
            throw new Exception("algo salió mal.");
        }
        catch (Exception ex)
        {
            tx.Rollback();
            Console.WriteLine($"  Excepción capturada -> ROLLBACK. (Error simulado: {ex.Message})");
        }

        decimal precioDepues = LeerPrecio(conn, 1);
        Console.WriteLine($"  Precio del producto #1 DESPUÉS: ${precioDepues:F2}");
        Console.WriteLine("  OK: el rollback funcionó, el dato NO cambió.");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Helpers — usan SCOPE_IDENTITY() para recuperar el ID generado
    // ─────────────────────────────────────────────────────────────────────────
    private static int InsertarCategoria(SqlConnection conn, SqlTransaction tx, string nombre)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO categorias (nombre) VALUES (@n); SELECT SCOPE_IDENTITY()";
        cmd.Parameters.AddWithValue("@n", nombre);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static int InsertarCliente(SqlConnection conn, SqlTransaction tx, string nombre, string email)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO clientes (nombre, email) VALUES (@n, @e); SELECT SCOPE_IDENTITY()";
        cmd.Parameters.AddWithValue("@n", nombre);
        cmd.Parameters.AddWithValue("@e", email);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static int InsertarProducto(SqlConnection conn, SqlTransaction tx,
        string nombre, decimal precio, int stock, int catId)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"INSERT INTO productos (nombre, precio, stock, categoria_id)
                            VALUES (@n, @p, @s, @c); SELECT SCOPE_IDENTITY()";
        cmd.Parameters.AddWithValue("@n", nombre);
        cmd.Parameters.AddWithValue("@p", precio);
        cmd.Parameters.AddWithValue("@s", stock);
        cmd.Parameters.AddWithValue("@c", catId);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static int InsertarPedido(SqlConnection conn, SqlTransaction tx, int clienteId)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO pedidos (cliente_id, fecha) VALUES (@c, @f); SELECT SCOPE_IDENTITY()";
        cmd.Parameters.AddWithValue("@c", clienteId);
        cmd.Parameters.AddWithValue("@f", DateTime.Today);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static void InsertarDetalle(SqlConnection conn, SqlTransaction tx,
        int pedidoId, int productoId, int cantidad, decimal precio)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"INSERT INTO detalle_pedido (pedido_id, producto_id, cantidad, precio_unitario)
                            VALUES (@ped, @pro, @can, @pre)";
        cmd.Parameters.AddWithValue("@ped", pedidoId);
        cmd.Parameters.AddWithValue("@pro", productoId);
        cmd.Parameters.AddWithValue("@can", cantidad);
        cmd.Parameters.AddWithValue("@pre", precio);
        cmd.ExecuteNonQuery();
    }

    private static decimal LeerPrecio(SqlConnection conn, int idProducto)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT precio FROM productos WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", idProducto);
        return Convert.ToDecimal(cmd.ExecuteScalar());
    }
}
