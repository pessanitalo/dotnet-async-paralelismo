using System.Collections.Concurrent;
using System.Diagnostics;
using Catalogo.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Catalogo.Api.Controllers;

[ApiController]
[Route("api/relatorios")]
public class RelatoriosController(AppDbContext db) : ControllerBase
{
    private static readonly string[] Categorias = ["Eletrônicos", "Livros", "Casa", "Esporte", "Moda", "Games", "Jardim", "Ferramentas"];

    private record ItemArtificial(string Categoria, decimal Preco, int Quantidade);

    /// <summary>Valor em estoque (Preco * Quantidade) por categoria, calculado a partir do banco.</summary>
    [HttpGet("valor-estoque-por-categoria")]
    public async Task<ActionResult<Dictionary<string, decimal>>> ValorEstoquePorCategoria(CancellationToken ct)
    {
        // Trabalho de I/O: async/await. A soma em si é barata, quem demora é o banco.
        var itens = await db.Produtos.AsNoTracking()
            .Where(p => p.Estoque != null)
            .Select(p => new { p.Categoria, Valor = p.Preco * p.Estoque!.Quantidade })
            .ToListAsync(ct);

        return itens.GroupBy(i => i.Categoria)
            .OrderBy(g => g.Key)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.Valor));
    }

    /// <summary>Compara sequencial, PLINQ e Parallel.ForEach na mesma agregação (trabalho de CPU).</summary>
    [HttpGet("benchmark")]
    public ActionResult<object> Benchmark([FromQuery] int quantidade = 2_000_000)
    {
        if (quantidade is < 1 or > 20_000_000)
            return BadRequest("quantidade deve estar entre 1 e 20.000.000.");

        var itens = GerarItens(quantidade);

        var sw = Stopwatch.StartNew();
        var sequencial = Sequencial(itens);
        var tempoSequencial = sw.ElapsedMilliseconds;

        sw.Restart();
        var plinq = Plinq(itens);
        var tempoPlinq = sw.ElapsedMilliseconds;

        sw.Restart();
        var parallelFor = ParallelForEach(itens);
        var tempoParallel = sw.ElapsedMilliseconds;

        // decimal soma de forma exata, então a ordem das somas não altera o resultado
        var identicos = Igual(sequencial, plinq) && Igual(sequencial, parallelFor);

        return new
        {
            quantidade,
            nucleos = Environment.ProcessorCount,
            identicos,
            tempoMs = new { sequencial = tempoSequencial, plinq = tempoPlinq, parallelForEach = tempoParallel },
            resultado = sequencial.OrderBy(k => k.Key).ToDictionary(k => k.Key, k => k.Value)
        };
    }

    private static List<ItemArtificial> GerarItens(int quantidade)
    {
        var rnd = new Random(42); // semente fixa: resultados repetíveis
        var lista = new List<ItemArtificial>(quantidade);
        for (var i = 0; i < quantidade; i++)
            lista.Add(new ItemArtificial(
                Categorias[rnd.Next(Categorias.Length)],
                Math.Round(10m + (decimal)rnd.NextDouble() * 490m, 2),
                rnd.Next(0, 101)));
        return lista;
    }

    private static Dictionary<string, decimal> Sequencial(List<ItemArtificial> itens)
    {
        var resultado = new Dictionary<string, decimal>();
        foreach (var i in itens)
            resultado[i.Categoria] = resultado.GetValueOrDefault(i.Categoria) + i.Preco * i.Quantidade;
        return resultado;
    }

    private static Dictionary<string, decimal> Plinq(List<ItemArtificial> itens) =>
        itens.AsParallel()
            .GroupBy(i => i.Categoria)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.Preco * i.Quantidade));

    private static Dictionary<string, decimal> ParallelForEach(List<ItemArtificial> itens)
    {
        var total = new ConcurrentDictionary<string, decimal>();

        Parallel.ForEach(
            itens,
            localInit: () => new Dictionary<string, decimal>(),   // acumulador por thread, sem disputa
            body: (item, _, local) =>
            {
                local[item.Categoria] = local.GetValueOrDefault(item.Categoria) + item.Preco * item.Quantidade;
                return local;
            },
            localFinally: local =>
            {
                // Mescla uma vez por thread; AddOrUpdate é atômico por chave
                foreach (var (cat, valor) in local)
                    total.AddOrUpdate(cat, valor, (_, atual) => atual + valor);
            });

        return new Dictionary<string, decimal>(total);
    }

    private static bool Igual(Dictionary<string, decimal> a, Dictionary<string, decimal> b) =>
        a.Count == b.Count && a.All(kv => b.TryGetValue(kv.Key, out var v) && v == kv.Value);
}
