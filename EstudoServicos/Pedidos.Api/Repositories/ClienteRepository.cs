using Microsoft.EntityFrameworkCore;
using Pedidos.Api.Data;
using Pedidos.Api.Interfaces;
using Pedidos.Api.Models;

namespace Pedidos.Api.Repositories;

public class ClienteRepository(AppDbContext db) : IClienteRepository
{
    public Task<List<Cliente>> ListarAsync(CancellationToken ct) =>
        db.Clientes.AsNoTracking().OrderBy(c => c.Id).ToListAsync(ct);

    public Task<Cliente?> ObterPorIdAsync(int id, CancellationToken ct) =>
        db.Clientes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
}
