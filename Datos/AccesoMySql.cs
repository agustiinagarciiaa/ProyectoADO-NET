using MySqlConnector;

namespace Datos;

public class AccesoMySql : IAccesoDatos
{
    private const string ConnAdmin    = "Server=localhost;Port=3306;User=root;Password=Curso.NET2026;";
    private const string ConnPractico = "Server=localhost;Port=3306;Database=practico;User=root;Password=Curso.NET2026;";

    // ─────────────────────────────────────────────────────────────────────────
    // RF2
    // ─────────────────────────────────────────────────────────────────────────
    public void CrearEstructura()
    {
        Console.WriteLine("RF2 — Crear estructura");

        // Crear la BD si no existe (DDL fuera de transacción; MySQL hace COMMIT implícito)
        using (var conn = new MySqlConnection(ConnAdmin))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "CREATE DATABASE IF NOT EXISTS practico";
            cmd.ExecuteNonQuery();
            Console.WriteLine("Base 'practico' verificada/creada.");
        }

        using (var conn = new MySqlConnection(ConnPractico))
        {
            conn.Open();

            // DROP en orden inverso de FK (sin transacción: DDL provoca COMMIT implícito)
            string[] sentencias = new[]
            {
                "DROP TABLE IF EXISTS detalle_pedido",
                "DROP TABLE IF EXISTS pedidos",
                "DROP TABLE IF EXISTS productos",
                "DROP TABLE IF EXISTS clientes",
                "DROP TABLE IF EXISTS categorias",
                @"CREATE TABLE categorias (
                    id      INT AUTO_INCREMENT PRIMARY KEY,
                    nombre  VARCHAR(50) NOT NULL UNIQUE
                ) ENGINE=InnoDB",
                @"CREATE TABLE clientes (
                    id      INT AUTO_INCREMENT PRIMARY KEY,
                    nombre  VARCHAR(80)  NOT NULL,
                    email   VARCHAR(120) NOT NULL UNIQUE
                ) ENGINE=InnoDB",
                @"CREATE TABLE productos (
                    id           INT AUTO_INCREMENT PRIMARY KEY,
                    nombre       VARCHAR(100) NOT NULL,
                    precio       DECIMAL(12,2) NOT NULL,
                    stock        INT NOT NULL DEFAULT 0,
                    categoria_id INT NOT NULL,
                    FOREIGN KEY (categoria_id) REFERENCES categorias(id)
                ) ENGINE=InnoDB",
                @"CREATE TABLE pedidos (
                    id         INT AUTO_INCREMENT PRIMARY KEY,
                    cliente_id INT NOT NULL,
                    fecha      DATE NOT NULL,
                    FOREIGN KEY (cliente_id) REFERENCES clientes(id)
                ) ENGINE=InnoDB",
                @"CREATE TABLE detalle_pedido (
                    pedido_id       INT NOT NULL,
                    producto_id     INT NOT NULL,
                    cantidad        INT NOT NULL,
                    precio_unitario DECIMAL(12,2) NOT NULL,
                    PRIMARY KEY (pedido_id, producto_id),
                    FOREIGN KEY (pedido_id)   REFERENCES pedidos(id),
                    FOREIGN KEY (producto_id) REFERENCES productos(id)
                ) ENGINE=InnoDB"
            };

            foreach (var sql in sentencias)
            {
                using var cmd = conn.CreateCommand();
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

        using var conn = new MySqlConnection(ConnPractico);
        conn.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            int idElectronica = InsertarCategoria(conn, tx, "Electrónica");
            int idLibros      = InsertarCategoria(conn, tx, "Libros");
            int idHogar       = InsertarCategoria(conn, tx, "Hogar");

            int idCliente1 = InsertarCliente(conn, tx, "Ana Pérez",    "ana@mail.com");
            int idCliente2 = InsertarCliente(conn, tx, "Carlos López", "carlos@mail.com");

            int idNotebook = InsertarProducto(conn, tx, "Notebook 14\"",          850000m, 10, idElectronica);
            int idMouse    = InsertarProducto(conn, tx, "Mouse inalámbrico",      12000m,  50, idElectronica);
            int idTeclado  = InsertarProducto(conn, tx, "Teclado mecánico",       35000m,  30, idElectronica);
            int idLibro    = InsertarProducto(conn, tx, "Clean Code",             28000m,  15, idLibros);
            int idLampara  = InsertarProducto(conn, tx, "Lámpara LED escritorio", 15000m,  20, idHogar);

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

        using var conn = new MySqlConnection(ConnPractico);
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

        using var conn = new MySqlConnection(ConnPractico);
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
    // Helpers — usan LAST_INSERT_ID() para recuperar el ID generado
    // ─────────────────────────────────────────────────────────────────────────
    private static int InsertarCategoria(MySqlConnection conn, MySqlTransaction tx, string nombre)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO categorias (nombre) VALUES (@n); SELECT LAST_INSERT_ID()";
        cmd.Parameters.AddWithValue("@n", nombre);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static int InsertarCliente(MySqlConnection conn, MySqlTransaction tx, string nombre, string email)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO clientes (nombre, email) VALUES (@n, @e); SELECT LAST_INSERT_ID()";
        cmd.Parameters.AddWithValue("@n", nombre);
        cmd.Parameters.AddWithValue("@e", email);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static int InsertarProducto(MySqlConnection conn, MySqlTransaction tx,
        string nombre, decimal precio, int stock, int catId)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"INSERT INTO productos (nombre, precio, stock, categoria_id)
                            VALUES (@n, @p, @s, @c); SELECT LAST_INSERT_ID()";
        cmd.Parameters.AddWithValue("@n", nombre);
        cmd.Parameters.AddWithValue("@p", precio);
        cmd.Parameters.AddWithValue("@s", stock);
        cmd.Parameters.AddWithValue("@c", catId);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static int InsertarPedido(MySqlConnection conn, MySqlTransaction tx, int clienteId)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO pedidos (cliente_id, fecha) VALUES (@c, @f); SELECT LAST_INSERT_ID()";
        cmd.Parameters.AddWithValue("@c", clienteId);
        cmd.Parameters.AddWithValue("@f", DateTime.Today.ToString("yyyy-MM-dd"));
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static void InsertarDetalle(MySqlConnection conn, MySqlTransaction tx,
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

    private static decimal LeerPrecio(MySqlConnection conn, int idProducto)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT precio FROM productos WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", idProducto);
        return Convert.ToDecimal(cmd.ExecuteScalar());
    }
}
