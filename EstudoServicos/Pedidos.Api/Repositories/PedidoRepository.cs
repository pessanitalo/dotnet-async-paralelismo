using Microsoft.EntityFrameworkCore;
using Pedidos.Api.Data;
using Pedidos.Api.Interfaces;
using Pedidos.Api.Models;

namespace Pedidos.Api.Repositories;

public class PedidoRepository(AppDbContext db) : IPedidoRepository
{
    public async Task<Pedido> AdicionarAsync(Pedido pedido, CancellationToken ct)
    {
        db.Pedidos.Add(pedido);
        await db.SaveChangesAsync(ct); // pedido, itens e pagamento na mesma transação
        return pedido;
    }

    public Task<Pedido?> ObterAsync(int id, CancellationToken ct) =>
        db.Pedidos.AsNoTracking()
            .Include(p => p.Itens)
            .Include(p => p.Pagamento)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<List<int>> ListarPendentesAsync(CancellationToken ct) =>
        db.Pedidos.AsNoTracking()
            .Where(p => p.Status == StatusPedido.Pendente)
            .OrderBy(p => p.Id)
            .Select(p => p.Id)
            .ToListAsync(ct);

    public async Task<bool> FinalizarAsync(int pedidoId, bool aprovado, string? motivo, CancellationToken ct)
    {
        var pedido = await db.Pedidos.Include(p => p.Pagamento).FirstOrDefaultAsync(p => p.Id == pedidoId, ct);
        if (pedido is null || pedido.Status != StatusPedido.Pendente) return false;

        pedido.Status = aprovado ? StatusPedido.Pago : StatusPedido.Cancelado;

        if (pedido.Pagamento is { } pagamento)
        {
            pagamento.Status = aprovado ? StatusPagamento.Aprovado : StatusPagamento.Recusado;
            pagamento.MotivoRecusa = aprovado ? null : motivo?[..Math.Min(motivo.Length, 300)];
            pagamento.ProcessadoEm = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        return true;
    }
}
