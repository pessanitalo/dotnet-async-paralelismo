using System.Diagnostics;
using System.Threading.Channels;
using Pedidos.Api.Interfaces;
using Pedidos.Api.Repositories;

namespace Pedidos.Api.Workers;

// Consumidor do Channel<int> (ids de pedidos aguardando pagamento).
// Vários leitores em paralelo; o número deles é o limite de pagamentos simultâneos.
public class PagamentoWorker(
    Channel<int> canal,
    IServiceScopeFactory escopos,
    IConfiguration config,
    ILogger<PagamentoWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken parada)
    {
        var leitores = config.GetValue("Pagamento:Leitores", 3);
        log.LogInformation("PagamentoWorker iniciado com {Leitores} leitores.", leitores);

        var tarefas = Enumerable.Range(1, leitores).Select(n => LerAsync(n, parada)).ToList();
        tarefas.Add(RecuperarPendentesAsync(parada));

        await Task.WhenAll(tarefas);
    }

    // O canal vive em memória: pedidos que ficaram Pendentes antes de um restart voltam para a fila.
    private async Task RecuperarPendentesAsync(CancellationToken parada)
    {
        try
        {
            using var escopo = escopos.CreateScope();
            var pedidos = escopo.ServiceProvider.GetRequiredService<IPedidoRepository>();

            var pendentes = await pedidos.ListarPendentesAsync(parada);
            foreach (var id in pendentes)
                await canal.Writer.WriteAsync(id, parada);

            if (pendentes.Count > 0)
                log.LogInformation("{Qtd} pedidos pendentes recolocados na fila.", pendentes.Count);
        }
        catch (OperationCanceledException) when (parada.IsCancellationRequested) { }
        catch (Exception ex)
        {
            log.LogError(ex, "Falha ao recuperar pedidos pendentes.");
        }
    }

    private async Task LerAsync(int leitor, CancellationToken parada)
    {
        try
        {
            await foreach (var pedidoId in canal.Reader.ReadAllAsync(parada))
            {
                try
                {
                    await ProcessarAsync(leitor, pedidoId, parada);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Um pedido com erro não pode derrubar o leitor.
                    log.LogError(ex, "Leitor {Leitor}: erro ao processar o pedido {PedidoId}.", leitor, pedidoId);
                }
            }
        }
        catch (OperationCanceledException) when (parada.IsCancellationRequested) { }
    }

    private async Task ProcessarAsync(int leitor, int pedidoId, CancellationToken parada)
    {
        var sw = Stopwatch.StartNew();

        // DbContext é Scoped e não é thread-safe: um escopo (e um DbContext) por mensagem.
        using var escopo = escopos.CreateScope();
        var pedidos = escopo.ServiceProvider.GetRequiredService<IPedidoRepository>();
        var catalogo = escopo.ServiceProvider.GetRequiredService<ICatalogoClient>();

        var pedido = await pedidos.ObterAsync(pedidoId, parada);
        if (pedido is null || pedido.Status != Models.StatusPedido.Pendente) return; // já tratado

        var (aprovado, motivo) = await PagamentoSimulador.ProcessarAsync(parada);

        if (!await pedidos.FinalizarAsync(pedidoId, aprovado, motivo, parada)) return;

        if (!aprovado)
        {
            try
            {
                await catalogo.EstornarAsync(pedidoId, CancellationToken.None);
            }
            catch (Exception ex)
            {
                log.LogError(ex, "Estorno do pedido {PedidoId} falhou; estoque precisa de reconciliação.", pedidoId);
            }
        }

        log.LogInformation("Leitor {Leitor}: pedido {PedidoId} {Resultado} em {Ms} ms.",
            leitor, pedidoId, aprovado ? "PAGO" : "CANCELADO", sw.ElapsedMilliseconds);
    }
}
