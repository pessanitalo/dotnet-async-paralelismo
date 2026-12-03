using Microsoft.EntityFrameworkCore;
using Pedidos.Api.Models;

namespace Pedidos.Api.Data;

public static class Seed
{
    public static async Task ExecutarAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (await db.Clientes.AnyAsync(ct)) return;

        string[] nomes = ["Ana Souza", "Bruno Lima", "Carla Dias", "Diego Rocha", "Elisa Prado"];
        db.Clientes.AddRange(nomes.Select(n => new Cliente
        {
            Nome = n,
            Email = $"{n.Split(' ')[0].ToLowerInvariant()}@exemplo.com"
        }));

        await db.SaveChangesAsync(ct);
    }
}
