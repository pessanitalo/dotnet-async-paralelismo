using Catalogo.Api.Data;
using Catalogo.Api.Interfaces;
using Catalogo.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Catalogo.Api.Repositories;

public class EstoqueRepository(AppDbContext db, IConfiguration config) : IEstoqueRepository
{
    private const int MaxTentativasOtimista = 10;

    public Task<Estoque?> ObterPorProdutoAsync(int produtoId, CancellationToken ct) =>
        db.Estoques.AsNoTracking().FirstOrDefaultAsync(e => e.ProdutoId == produtoId, ct);

    public async Task<Estoque?> ReporAsync(int produtoId, int quantidade, CancellationToken ct)
    {
        var estoque = await db.Estoques.FirstOrDefaultAsync(e => e.ProdutoId == produtoId, ct);
        if (estoque is null) return null;

        estoque.Quantidade += quantidade;
        estoque.AtualizadoEm = DateTime.UtcNow;

        db.Movimentacoes.Add(new MovimentacaoEstoque
        {
            ProdutoId = produtoId,
            Tipo = TipoMovimentacao.Entrada,
            Quantidade = quantidade
        });

        // Um único SaveChanges = uma transação: estoque e movimentação juntos.
        await db.SaveChangesAsync(ct);
        return estoque;
    }

    // ---------------------------------------------------------------- Reserva

    public Task<ResultadoReserva> ReservarAsync(int pedidoId, IReadOnlyList<ItemReserva> itens, CancellationToken ct)
    {
        // Junta itens repetidos do mesmo produto e ordena por id (ordem fixa de locks evita deadlock).
        var agrupados = itens
            .GroupBy(i => i.ProdutoId)
            .Select(g => new ItemReserva(g.Key, g.Sum(i => i.Quantidade)))
            .OrderBy(i => i.ProdutoId)
            .ToList();

        // Estratégia configurável (lida a cada chamada): "Pessimista" (padrão) ou "Otimista".
        var estrategia = config["Estoque:EstrategiaReserva"] ?? "Pessimista";

        return estrategia.Equals("Otimista", StringComparison.OrdinalIgnoreCase)
            ? ReservarOtimistaAsync(pedidoId, agrupados, ct)
            : ReservarPessimistaAsync(pedidoId, agrupados, ct);
    }

    // Bloqueio pessimista: SELECT ... FOR UPDATE trava as linhas até o fim da transação.
    // Quem chega depois espera, e já lê o valor atualizado.
    private async Task<ResultadoReserva> ReservarPessimistaAsync(int pedidoId, List<ItemReserva> itens, CancellationToken ct)
    {
        var ids = itens.Select(i => i.ProdutoId).ToArray();

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // xmin precisa estar no SELECT porque Versao é mapeada para ele.
        var estoques = await db.Estoques
            .FromSql($"""
                SELECT "ProdutoId", "Quantidade", "AtualizadoEm", xmin
                FROM catalogo.estoques
                WHERE "ProdutoId" = ANY({ids})
                ORDER BY "ProdutoId"
                FOR UPDATE
                """)
            .ToListAsync(ct);

        var resultado = await AplicarReservaAsync(pedidoId, itens, estoques, ct);
        if (resultado.Sucesso) await tx.CommitAsync(ct);
        return resultado; // sem commit, o dispose da transação faz rollback
    }

    // Concorrência otimista: lê sem travar e deixa o UPDATE falhar se o xmin mudou.
    // Em caso de conflito, recomeça do zero com dados novos (limite de tentativas).
    private async Task<ResultadoReserva> ReservarOtimistaAsync(int pedidoId, List<ItemReserva> itens, CancellationToken ct)
    {
        var ids = itens.Select(i => i.ProdutoId).ToArray();

        for (var tentativa = 1; tentativa <= MaxTentativasOtimista; tentativa++)
        {
            db.ChangeTracker.Clear(); // descarta o que foi lido na tentativa anterior

            var estoques = await db.Estoques.Where(e => ids.Contains(e.ProdutoId)).ToListAsync(ct);

            try
            {
                return await AplicarReservaAsync(pedidoId, itens, estoques, ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                // outra transação mexeu no estoque entre a leitura e o UPDATE: tenta de novo
            }
        }

        return new ResultadoReserva(false, [], $"Conflito de concorrência após {MaxTentativasOtimista} tentativas.");
    }

    // Parte comum: valida tudo e só então altera. Um SaveChanges = uma transação.
    private async Task<ResultadoReserva> AplicarReservaAsync(
        int pedidoId, List<ItemReserva> itens, List<Estoque> estoques, CancellationToken ct)
    {
        if (await db.Movimentacoes.AnyAsync(m => m.PedidoId == pedidoId && m.Tipo == TipoMovimentacao.Reserva, ct))
            return new ResultadoReserva(false, [], $"O pedido {pedidoId} já possui reserva de estoque.");

        var porProduto = estoques.ToDictionary(e => e.ProdutoId);

        var faltantes = itens
            .Where(i => !porProduto.TryGetValue(i.ProdutoId, out var e) || e.Quantidade < i.Quantidade)
            .Select(i => new Falta(i.ProdutoId, i.Quantidade, porProduto.TryGetValue(i.ProdutoId, out var e) ? e.Quantidade : 0))
            .ToList();

        if (faltantes.Count > 0) return new ResultadoReserva(false, faltantes);

        var agora = DateTime.UtcNow;
        foreach (var item in itens)
        {
            var estoque = porProduto[item.ProdutoId];
            estoque.Quantidade -= item.Quantidade;
            estoque.AtualizadoEm = agora;

            db.Movimentacoes.Add(new MovimentacaoEstoque
            {
                ProdutoId = item.ProdutoId,
                Tipo = TipoMovimentacao.Reserva,
                Quantidade = item.Quantidade,
                PedidoId = pedidoId
            });
        }

        await db.SaveChangesAsync(ct);
        return new ResultadoReserva(true, []);
    }

    // ---------------------------------------------------------------- Estorno

    public async Task<List<ItemEstornado>?> EstornarAsync(int pedidoId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var reservas = await db.Movimentacoes.AsNoTracking()
            .Where(m => m.PedidoId == pedidoId && m.Tipo == TipoMovimentacao.Reserva)
            .GroupBy(m => m.ProdutoId)
            .Select(g => new { ProdutoId = g.Key, Quantidade = g.Sum(m => m.Quantidade) })
            .OrderBy(r => r.ProdutoId)
            .ToListAsync(ct);

        if (reservas.Count == 0) return null;

        // Trava as linhas de estoque ANTES de checar estornos existentes: dois estornos
        // simultâneos do mesmo pedido são serializados e o segundo enxerga o primeiro.
        var ids = reservas.Select(r => r.ProdutoId).ToArray();
        var estoques = await db.Estoques
            .FromSql($"""
                SELECT "ProdutoId", "Quantidade", "AtualizadoEm", xmin
                FROM catalogo.estoques
                WHERE "ProdutoId" = ANY({ids})
                ORDER BY "ProdutoId"
                FOR UPDATE
                """)
            .ToDictionaryAsync(e => e.ProdutoId, ct);

        var jaEstornados = await db.Movimentacoes.AsNoTracking()
            .Where(m => m.PedidoId == pedidoId && m.Tipo == TipoMovimentacao.Estorno)
            .Select(m => m.ProdutoId)
            .ToListAsync(ct);

        var estornados = new List<ItemEstornado>();
        foreach (var r in reservas.Where(r => !jaEstornados.Contains(r.ProdutoId)))
        {
            var estoque = estoques[r.ProdutoId];
            estoque.Quantidade += r.Quantidade;
            estoque.AtualizadoEm = DateTime.UtcNow;

            db.Movimentacoes.Add(new MovimentacaoEstoque
            {
                ProdutoId = r.ProdutoId,
                Tipo = TipoMovimentacao.Estorno,
                Quantidade = r.Quantidade,
                PedidoId = pedidoId
            });
            estornados.Add(new ItemEstornado(r.ProdutoId, r.Quantidade));
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return estornados; // vazio quando já estava tudo estornado (idempotência)
    }
}
