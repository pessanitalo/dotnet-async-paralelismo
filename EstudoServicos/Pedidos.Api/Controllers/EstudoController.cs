using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Pedidos.Api.Interfaces;

namespace Pedidos.Api.Controllers;

// CÓDIGO DE ESTUDO (etapas 7 e 9), isolado neste arquivo e ativo só em Development.
// Para removê-lo, basta apagar este arquivo: nada mais depende dele.
[ApiController]
[Route("api/estudo")]
public class EstudoController(ICatalogoClient catalogo, IHostEnvironment env, ILogger<EstudoController> log) : ControllerBase
{
    // ------------------------------------------------------------ Etapa 9: condição de corrida

    private static int _contador;
    private static readonly object _trava = new();

    /// <summary>modo: sem-protecao | interlocked | lock</summary>
    private static bool Incrementar(string modo)
    {
        switch (modo)
        {
            case "sem-protecao":
                _contador++;                      // ler, somar e gravar são 3 passos: threads se atropelam
                return true;
            case "interlocked":
                Interlocked.Increment(ref _contador);   // uma instrução atômica da CPU
                return true;
            case "lock":
                lock (_trava) { _contador++; }          // só uma thread por vez na seção crítica
                return true;
            default:
                return false;
        }
    }

    [HttpPost("contador/incrementar")]
    public IActionResult IncrementarUm([FromQuery] string modo = "sem-protecao")
    {
        if (!env.IsDevelopment()) return NotFound();
        if (!Incrementar(modo)) return BadRequest("modo deve ser sem-protecao, interlocked ou lock.");
        return Ok(new { modo, contador = Volatile.Read(ref _contador) });
    }

    [HttpGet("contador")]
    public IActionResult Contador() =>
        env.IsDevelopment() ? Ok(new { contador = Volatile.Read(ref _contador) }) : NotFound();

    [HttpPost("contador/zerar")]
    public IActionResult Zerar()
    {
        if (!env.IsDevelopment()) return NotFound();
        Interlocked.Exchange(ref _contador, 0);
        return Ok(new { contador = 0 });
    }

    /// <summary>
    /// Mesmo experimento sem o ruído da rede: milhões de incrementos concorrentes com Parallel.For.
    /// Duas requisições HTTP quase nunca colidem; milhões de iterações em vários núcleos colidem o tempo todo.
    /// </summary>
    [HttpPost("contador/experimento")]
    public IActionResult Experimento([FromQuery] string modo = "sem-protecao", [FromQuery] int iteracoes = 1_000_000)
    {
        if (!env.IsDevelopment()) return NotFound();
        if (iteracoes is < 1 or > 50_000_000) return BadRequest("iteracoes deve estar entre 1 e 50.000.000.");
        if (modo is not ("sem-protecao" or "interlocked" or "lock"))
            return BadRequest("modo deve ser sem-protecao, interlocked ou lock.");

        Interlocked.Exchange(ref _contador, 0);
        var sw = Stopwatch.StartNew();
        Parallel.For(0, iteracoes, _ => Incrementar(modo));
        sw.Stop();

        var obtido = Volatile.Read(ref _contador);
        return Ok(new
        {
            modo,
            nucleos = Environment.ProcessorCount,
            esperado = iteracoes,
            obtido,
            perdidos = iteracoes - obtido,
            tempoMs = sw.ElapsedMilliseconds
        });
    }

    // ------------------------------------------------------------ Etapa 7: await sequencial x Task.WhenAll

    /// <summary>Busca N produtos no Catálogo de duas formas e compara o tempo.</summary>
    [HttpGet("busca-paralela")]
    public async Task<IActionResult> BuscaParalela([FromQuery] int quantidade = 20, CancellationToken ct = default)
    {
        if (!env.IsDevelopment()) return NotFound();
        if (quantidade is < 1 or > 200) return BadRequest("quantidade deve estar entre 1 e 200.");

        var ids = Enumerable.Range(0, quantidade).Select(i => i % 20 + 1).ToList();

        // Aquece a conexão para a primeira medição não pagar o custo de abrir o socket.
        await catalogo.ObterProdutoAsync(1, ct);

        var sw = Stopwatch.StartNew();
        foreach (var id in ids)
            await catalogo.ObterProdutoAsync(id, ct);   // uma de cada vez: tempos somam
        var sequencial = sw.ElapsedMilliseconds;

        sw.Restart();
        await Task.WhenAll(ids.Select(id => catalogo.ObterProdutoAsync(id, ct)));   // todas em voo ao mesmo tempo
        var paralelo = sw.ElapsedMilliseconds;

        log.LogInformation("Busca de {Qtd} produtos: foreach/await {Seq} ms x Task.WhenAll {Par} ms", quantidade, sequencial, paralelo);
        return Ok(new { quantidade, tempoMs = new { foreachAwait = sequencial, taskWhenAll = paralelo } });
    }
}
