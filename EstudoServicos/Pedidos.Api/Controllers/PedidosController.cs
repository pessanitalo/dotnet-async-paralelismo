using System.Diagnostics;
using System.Threading.Channels;
using Microsoft.AspNetCore.Mvc;
using Pedidos.Api.Interfaces;
using Pedidos.Api.Models;

namespace Pedidos.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PedidosController(
    IPedidoRepository pedidos,
    IClienteRepository clientes,
    ICatalogoClient catalogo,
    Channel<int> filaPagamento,
    ILogger<PedidosController> log) : ControllerBase
{
    [HttpGet("{id:int}")]
    public async Task<ActionResult<Pedido>> Obter(int id, CancellationToken ct)
    {
        var pedido = await pedidos.ObterAsync(id, ct);
        return pedido is null ? NotFound() : pedido;
    }

    [HttpPost]
    public async Task<IActionResult> Criar(CriarPedidoRequest req, CancellationToken ct)
    {
        if (req.Itens is not { Count: > 0 } || req.Itens.Any(i => i.Quantidade <= 0))
            return BadRequest("Informe ao menos um item e use quantidades maiores que zero.");
        if (await clientes.ObterPorIdAsync(req.ClienteId, ct) is null)
            return BadRequest($"Cliente {req.ClienteId} não encontrado.");

        // Itens repetidos do mesmo produto viram um só.
        var itens = req.Itens
            .GroupBy(i => i.ProdutoId)
            .Select(g => new ItemPedidoRequest(g.Key, g.Sum(i => i.Quantidade)))
            .ToList();

        // 1) Busca os produtos no Catálogo EM PARALELO: as chamadas são I/O e independentes,
        //    então o tempo total é o da mais lenta, não a soma de todas.
        ProdutoCatalogo?[] produtos;
        var sw = Stopwatch.StartNew();
        try
        {
            produtos = await Task.WhenAll(itens.Select(i => catalogo.ObterProdutoAsync(i.ProdutoId, ct)));
        }
        catch (Exception ex)
        {
            return FalhaDoCatalogo(ex, ct);
        }
        log.LogInformation("Busca de {Qtd} produtos no Catálogo com Task.WhenAll: {Ms} ms", itens.Count, sw.ElapsedMilliseconds);

        var invalidos = itens.Where((_, idx) => produtos[idx] is null or { Ativo: false })
            .Select(i => i.ProdutoId).ToList();
        if (invalidos.Count > 0)
            return BadRequest(new { erro = "Produtos inexistentes ou inativos.", produtosInvalidos = invalidos });

        // 2) Cria o pedido Pendente com foto de nome e preço do Catálogo.
        var pedido = new Pedido
        {
            ClienteId = req.ClienteId,
            Itens = itens.Select((i, idx) => new ItemPedido
            {
                ProdutoId = i.ProdutoId,
                NomeProduto = produtos[idx]!.Nome,
                Quantidade = i.Quantidade,
                PrecoUnitario = produtos[idx]!.Preco
            }).ToList()
        };
        pedido.Total = pedido.Itens.Sum(i => i.Quantidade * i.PrecoUnitario);
        pedido.Pagamento = new Pagamento { Valor = pedido.Total, Metodo = req.Metodo };

        await pedidos.AdicionarAsync(pedido, ct);

        // 3) Reserva o estoque no Catálogo. Se algo falhar daqui em diante, compensamos
        //    (saga simples): não existe transação única entre dois serviços.
        try
        {
            var reserva = await catalogo.ReservarAsync(
                pedido.Id, itens.Select(i => new ItemReservaCatalogo(i.ProdutoId, i.Quantidade)), ct);

            if (!reserva.Sucesso)
            {
                await CompensarAsync(pedido.Id, reserva.Erro ?? "Estoque insuficiente.");
                return Conflict(new { erro = reserva.Erro, faltantes = reserva.Faltantes });
            }

            // 4) O pagamento NÃO é processado aqui: o id entra na fila e o PagamentoWorker cuida dele.
            //    Se a fila estiver cheia, WriteAsync espera (backpressure) em vez de perder o pedido.
            await filaPagamento.Writer.WriteAsync(pedido.Id, ct);
        }
        catch (Exception ex)
        {
            // Resultado da reserva desconhecido (timeout, queda) ou erro no banco: desfaz tudo.
            await CompensarAsync(pedido.Id, $"Falha ao processar o pedido: {ex.Message}");
            return FalhaDoCatalogo(ex, ct);
        }

        // 202 Accepted: o pedido existe e o estoque está reservado, mas o pagamento ainda está pendente.
        var criado = await pedidos.ObterAsync(pedido.Id, ct);
        return Accepted($"/api/pedidos/{pedido.Id}", criado);
    }

    // Cancela o pedido e devolve o estoque. Usa CancellationToken.None de propósito:
    // se o cliente HTTP desistiu, a compensação ainda precisa terminar.
    private async Task CompensarAsync(int pedidoId, string motivo)
    {
        await pedidos.FinalizarAsync(pedidoId, false, motivo, CancellationToken.None);
        try
        {
            await catalogo.EstornarAsync(pedidoId, CancellationToken.None);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Estorno do pedido {PedidoId} falhou; estoque precisa de reconciliação.", pedidoId);
        }
    }

    private ObjectResult FalhaDoCatalogo(Exception ex, CancellationToken ct) => ex switch
    {
        TaskCanceledException when !ct.IsCancellationRequested =>
            StatusCode(StatusCodes.Status504GatewayTimeout, "Timeout ao consultar o Catálogo."),
        HttpRequestException =>
            StatusCode(StatusCodes.Status502BadGateway, $"Catálogo indisponível: {ex.Message}"),
        OperationCanceledException =>
            StatusCode(499, "Requisição cancelada pelo cliente."),
        _ => StatusCode(StatusCodes.Status500InternalServerError, "Erro ao processar o pedido.")
    };
}
