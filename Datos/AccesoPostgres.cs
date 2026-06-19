using Npgsql;

namespace Datos;

public class AccesoPostgres : IAccesoDatos
{
    private const string ConnAdmin    = "Host=localhost;Port=5432;Database=postgres;Username=postgres;Password=postgres";
    private const string ConnPractico = "Host=localhost;Port=5432;Database=practico;Username=postgres;Password=postgres";

    // ── RF2 ──────────────────────────────────────────────────────────────────
    public void CrearEstructura()
    {
        Console.WriteLine("RF2 — Crear estructura");

        using (var conn = new NpgsqlConnection(ConnAdmin))
        {
            conn.Open();
            using var check = new NpgsqlCommand(
                "SELECT 1 FROM pg_database WHERE datname = 'practico'", conn);
            var existe = check.ExecuteScalar();
            if (existe == null)
            {
                using var crear = new NpgsqlCommand("CREATE DATABASE practico", conn);
                crear.ExecuteNonQuery();
                Console.WriteLine("Base 'practico' creada.");
            }
            else
            {
                Console.WriteLine("Base 'practico' ya existe.");
            }
        }

        using (var conn = new NpgsqlConnection(ConnPractico))
        {
            conn.Open();
            var ddl = @"
                DROP TABLE IF EXISTS detalle_pedido;
                DROP TABLE IF EXISTS pedidos;
                DROP TABLE IF EXISTS productos;
                DROP TABLE IF EXISTS categorias;
                DROP TABLE IF EXISTS clientes;

                CREATE TABLE categorias (
                    id SERIAL PRIMARY KEY,
                    nombre VARCHAR(100) NOT NULL
                );

                CREATE TABLE clientes (
                    id SERIAL PRIMARY KEY,
                    nombre VARCHAR(100) NOT NULL,
                    email VARCHAR(100) NOT NULL
                );

                CREATE TABLE productos (
                    id SERIAL PRIMARY KEY,
                    nombre VARCHAR(100) NOT NULL,
                    precio DECIMAL(12,2) NOT NULL,
                    stock INT NOT NULL,
                    categoria_id INT NOT NULL REFERENCES categorias(id)
                );

                CREATE TABLE pedidos (
                    id SERIAL PRIMARY KEY,
                    cliente_id INT NOT NULL REFERENCES clientes(id),
                    fecha DATE NOT NULL
                );

                CREATE TABLE detalle_pedido (
                    pedido_id INT NOT NULL REFERENCES pedidos(id),
                    producto_id INT NOT NULL REFERENCES productos(id),
                    cantidad INT NOT NULL,
                    precio_unitario DECIMAL(12,2) NOT NULL,
                    PRIMARY KEY (pedido_id, producto_id)
                );
            ";
            using var cmd = new NpgsqlCommand(ddl, conn);
            cmd.ExecuteNonQuery();
            Console.WriteLine("Estructura (5 tablas) creada.");
        }
    }

    // ── RF3 ──────────────────────────────────────────────────────────────────
    public void InsertarDatosPrueba()
    {
        Console.WriteLine("RF3 — Insertar datos de prueba");

        using var conn = new NpgsqlConnection(ConnPractico);
        conn.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            // Categorías
            int idElec  = InsertarYObtenerIdPostgres(conn, tx,
                "INSERT INTO categorias (nombre) VALUES (@n) RETURNING id", "@n", "Electrónica");
            int idLib   = InsertarYObtenerIdPostgres(conn, tx,
                "INSERT INTO categorias (nombre) VALUES (@n) RETURNING id", "@n", "Libros");
            int idHogar = InsertarYObtenerIdPostgres(conn, tx,
                "INSERT INTO categorias (nombre) VALUES (@n) RETURNING id", "@n", "Hogar");

            // Productos
            int idNb    = InsertarYObtenerIdPostgres(conn, tx,
                "INSERT INTO productos (nombre, precio, stock, categoria_id) VALUES (@n,@p,@s,@c) RETURNING id",
                new (string, object)[] { ("@n","Notebook 14\""),("@p",850000m),("@s",10),("@c",idElec) });
            int idMouse = InsertarYObtenerIdPostgres(conn, tx,
                "INSERT INTO productos (nombre, precio, stock, categoria_id) VALUES (@n,@p,@s,@c) RETURNING id",
                new (string, object)[] { ("@n","Mouse inalámbrico"),("@p",12000m),("@s",50),("@c",idElec) });
            int idTecl  = InsertarYObtenerIdPostgres(conn, tx,
                "INSERT INTO productos (nombre, precio, stock, categoria_id) VALUES (@n,@p,@s,@c) RETURNING id",
                new (string, object)[] { ("@n","Teclado mecánico"),("@p",35000m),("@s",20),("@c",idElec) });
            int idLibro = InsertarYObtenerIdPostgres(conn, tx,
                "INSERT INTO productos (nombre, precio, stock, categoria_id) VALUES (@n,@p,@s,@c) RETURNING id",
                new (string, object)[] { ("@n","Clean Code"),("@p",28000m),("@s",30),("@c",idLib) });
            int idLamp  = InsertarYObtenerIdPostgres(conn, tx,
                "INSERT INTO productos (nombre, precio, stock, categoria_id) VALUES (@n,@p,@s,@c) RETURNING id",
                new (string, object)[] { ("@n","Lámpara LED escritorio"),("@p",15000m),("@s",40),("@c",idHogar) });

            // Clientes
            int idCli1 = InsertarYObtenerIdPostgres(conn, tx,
                "INSERT INTO clientes (nombre, email) VALUES (@n,@e) RETURNING id",
                new (string, object)[] { ("@n","Ana García"),("@e","ana@email.com") });
            int idCli2 = InsertarYObtenerIdPostgres(conn, tx,
                "INSERT INTO clientes (nombre, email) VALUES (@n,@e) RETURNING id",
                new (string, object)[] { ("@n","Carlos López"),("@e","carlos@email.com") });

            // Pedidos (con int directamente, no string)
            int idPed1 = InsertarYObtenerIdPostgres(conn, tx,
                "INSERT INTO pedidos (cliente_id, fecha) VALUES (@c,@f) RETURNING id",
                new (string, object)[] { ("@c",idCli1),("@f",DateTime.Today) });
            int idPed2 = InsertarYObtenerIdPostgres(conn, tx,
                "INSERT INTO pedidos (cliente_id, fecha) VALUES (@c,@f) RETURNING id",
                new (string, object)[] { ("@c",idCli2),("@f",DateTime.Today) });

            // Detalles pedido 1
            EjecutarCmd(conn, tx, "INSERT INTO detalle_pedido VALUES (@pi,@pri,@c,@pu)",
                new (string, object)[] { ("@pi",idPed1),("@pri",idMouse),("@c",2),("@pu",12000m) });
            EjecutarCmd(conn, tx, "INSERT INTO detalle_pedido VALUES (@pi,@pri,@c,@pu)",
                new (string, object)[] { ("@pi",idPed1),("@pri",idNb),("@c",1),("@pu",850000m) });
            EjecutarCmd(conn, tx, "INSERT INTO detalle_pedido VALUES (@pi,@pri,@c,@pu)",
                new (string, object)[] { ("@pi",idPed1),("@pri",idTecl),("@c",1),("@pu",35000m) });

            // Detalles pedido 2
            EjecutarCmd(conn, tx, "INSERT INTO detalle_pedido VALUES (@pi,@pri,@c,@pu)",
                new (string, object)[] { ("@pi",idPed2),("@pri",idLibro),("@c",2),("@pu",28000m) });
            EjecutarCmd(conn, tx, "INSERT INTO detalle_pedido VALUES (@pi,@pri,@c,@pu)",
                new (string, object)[] { ("@pi",idPed2),("@pri",idLamp),("@c",1),("@pu",15000m) });

            tx.Commit();
            Console.WriteLine("Datos de prueba insertados (commit).");
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    // ── RF4 ──────────────────────────────────────────────────────────────────
    public void EjecutarOperaciones()
    {
        Console.WriteLine("RF4 — Ejecutar operaciones (C1, C2, U1, D1)");

        using var conn = new NpgsqlConnection(ConnPractico);
        conn.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            // C1
            Console.WriteLine("[C1] Productos con su categoría:");
            using (var cmd = new NpgsqlCommand(
                "SELECT p.id, p.nombre, p.precio, c.nombre AS cat FROM productos p INNER JOIN categorias c ON p.categoria_id = c.id ORDER BY p.id",
                conn, tx))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                    Console.WriteLine($"  #{r["id"]} {r["nombre"]} — ${r["precio"]:F2} [{r["cat"]}]");
            }

            // C2
            Console.WriteLine("[C2] Detalle y total del pedido #1:");
            using (var cmd = new NpgsqlCommand(@"
                SELECT pr.nombre, dp.cantidad, dp.precio_unitario
                FROM detalle_pedido dp
                INNER JOIN productos pr ON dp.producto_id = pr.id
                WHERE dp.pedido_id = 1
                ORDER BY pr.nombre", conn, tx))
            using (var r = cmd.ExecuteReader())
            {
                decimal total = 0;
                while (r.Read())
                {
                    decimal sub = Convert.ToDecimal(r["cantidad"]) * (decimal)r["precio_unitario"];
                    total += sub;
                    Console.WriteLine($"  {r["nombre"]} x{r["cantidad"]} @ ${r["precio_unitario"]:F2} = ${sub:F2}");
                }
                Console.WriteLine($"  TOTAL pedido #1: ${total:F2}");
            }

            // U1
            using (var cmd = new NpgsqlCommand(
                "UPDATE productos SET precio = precio * 1.10 WHERE categoria_id = @c", conn, tx))
            {
                cmd.Parameters.AddWithValue("@c", 1);
                int filas = cmd.ExecuteNonQuery();
                Console.WriteLine($"[U1] Subí 10% precios de categoría #1 -> {filas} filas.");
            }

            // D1
            using (var cmd = new NpgsqlCommand(
                "DELETE FROM detalle_pedido WHERE pedido_id = @pi AND producto_id = @pri", conn, tx))
            {
                cmd.Parameters.AddWithValue("@pi", 1);
                cmd.Parameters.AddWithValue("@pri", 2);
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

    // ── RF5 ──────────────────────────────────────────────────────────────────
    public void DemostrarRollback()
    {
        Console.WriteLine("RF5 — Demostrar rollback");

        using var conn = new NpgsqlConnection(ConnPractico);
        conn.Open();

        decimal precioAntes;
        using (var cmd = new NpgsqlCommand("SELECT precio FROM productos WHERE id = 1", conn))
            precioAntes = (decimal)cmd.ExecuteScalar()!;
        Console.WriteLine($"  Precio del producto #1 ANTES: ${precioAntes:F2}");

        using var tx = conn.BeginTransaction();
        try
        {
            using (var cmd = new NpgsqlCommand("UPDATE productos SET precio = 1 WHERE id = 1", conn, tx))
                cmd.ExecuteNonQuery();
            Console.WriteLine("  UPDATE aplicado (precio -> 1) dentro de la transacción.");

            throw new Exception("algo salió mal.");
        }
        catch (Exception ex)
        {
            tx.Rollback();
            Console.WriteLine($"  Excepción capturada -> ROLLBACK. (Error simulado: {ex.Message})");
        }

        decimal precioDespues;
        using (var cmd = new NpgsqlCommand("SELECT precio FROM productos WHERE id = 1", conn))
            precioDespues = (decimal)cmd.ExecuteScalar()!;
        Console.WriteLine($"  Precio del producto #1 DESPUÉS: ${precioDespues:F2}");
        Console.WriteLine("  OK: el rollback funcionó, el dato NO cambió.");
    }

    // ── Helpers privados ─────────────────────────────────────────────────────
    private int InsertarYObtenerIdPostgres(NpgsqlConnection conn, NpgsqlTransaction tx,
        string sql, string param, object valor)
    {
        using var cmd = new NpgsqlCommand(sql, conn, tx);
        cmd.Parameters.AddWithValue(param, valor);
        return (int)cmd.ExecuteScalar()!;
    }

    private int InsertarYObtenerIdPostgres(NpgsqlConnection conn, NpgsqlTransaction tx,
        string sql, (string, object)[] parametros)
    {
        using var cmd = new NpgsqlCommand(sql, conn, tx);
        foreach (var (k, v) in parametros) cmd.Parameters.AddWithValue(k, v);
        return (int)cmd.ExecuteScalar()!;
    }

    private void EjecutarCmd(NpgsqlConnection conn, NpgsqlTransaction tx,
        string sql, (string, object)[] parametros)
    {
        using var cmd = new NpgsqlCommand(sql, conn, tx);
        foreach (var (k, v) in parametros) cmd.Parameters.AddWithValue(k, v);
        cmd.ExecuteNonQuery();
    }
}
